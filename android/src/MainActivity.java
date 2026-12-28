package app.netwatch.companion;

import android.app.*;
import android.content.*;
import android.graphics.*;
import android.graphics.drawable.GradientDrawable;
import android.net.*;
import android.os.Bundle;
import android.text.*;
import android.view.*;
import android.widget.*;
import org.json.*;
import java.util.*;

public class MainActivity extends Activity {
    static final int WHITE=0xfff5f8ff, GOLD=0xfff7cb70, MINT=0xff83ecde, DIM=0xffb5c6dc, PANEL=0xff1b2d45, NAVY=0xff101827;
    JSONArray entries;
    String project=null;
    SharedPreferences prefs;
    LinearLayout body,list;
    TextView status,selector;
    EditText search;
    int dp(int x){return Math.round(x*getResources().getDisplayMetrics().density);}
    LinearLayout box(boolean horizontal){
        LinearLayout v=new LinearLayout(this);
        v.setOrientation(horizontal?LinearLayout.HORIZONTAL:LinearLayout.VERTICAL);
        v.setGravity(Gravity.CENTER_VERTICAL);return v;
    }
    void tile(View v,int color){
        GradientDrawable bg=new GradientDrawable();bg.setColor(color);bg.setCornerRadius(dp(14));v.setBackground(bg);
        v.setPadding(dp(15),dp(12),dp(15),dp(12));
    }
    TextView label(LinearLayout parent,String value,int size,int color){
        TextView t=new TextView(this);t.setText(value);t.setTextSize(size);t.setTextColor(color);
        if(size>=19)t.setTypeface(Typeface.DEFAULT_BOLD);
        t.setPadding(0,dp(4),0,dp(4));parent.addView(t);return t;
    }
    TextView action(LinearLayout parent,String value,View.OnClickListener listener){
        TextView v=label(parent,value,15,NAVY);tile(v,GOLD);v.setGravity(Gravity.CENTER);v.setMinHeight(dp(48));
        v.setTypeface(Typeface.DEFAULT_BOLD);v.setFocusable(true);v.setOnClickListener(listener);return v;
    }
    EditText field(LinearLayout parent,String hint,String value){
        EditText v=new EditText(this);v.setSingleLine();v.setTextSize(16);v.setHint(hint);v.setText(value);
        v.setFilters(new InputFilter[]{new InputFilter.LengthFilter(80)});v.setMinHeight(dp(48));
        v.setImportantForAutofill(View.IMPORTANT_FOR_AUTOFILL_NO);
        parent.addView(v);return v;
    }
    void gap(LinearLayout p){p.addView(new Space(this),1,dp(12));}
    protected void onCreate(Bundle state){
        super.onCreate(state);
        prefs=getSharedPreferences("profiles",MODE_PRIVATE);
        try{entries=new JSONArray(prefs.getString("rows","[]"));}
        catch(JSONException e){new AlertDialog.Builder(this).setMessage("Profile data could not be read. No records were changed.").setCancelable(false).setPositiveButton("Close",(d,i)->finish()).show();return;}
        project=state==null?null:state.getString("project");
        ScrollView root=new ScrollView(this);root.setFitsSystemWindows(true);
        body=box(false);body.setPadding(dp(18),dp(16),dp(18),dp(24));root.addView(body);setContentView(root);
        LinearLayout top=box(true);body.addView(top);
        ImageView logo=new ImageView(this);logo.setImageResource(R.drawable.shield);top.addView(logo,dp(44),dp(44));
        TextView brand=label(top," NetWatch",24,WHITE);brand.setLayoutParams(new LinearLayout.LayoutParams(0,-2,1));
        TextView help=action(top,"?",v->new AlertDialog.Builder(this).setTitle("Project inventory").setMessage("Profiles are saved only on this phone. Add a row per router and project. Matching IP addresses can be used in different projects. VPN and proxy names describe intended assignments only. This app cannot change routes or verify remote connections. Tap a card to edit or delete it.").setPositiveButton("OK",null).show());
        help.setContentDescription("How profiles work");
        gap(body);status=label(body,"",14,MINT);tile(status,PANEL);
        gap(body);label(body,"Project routers",25,WHITE);
        label(body,"Local inventory  •  No router sign-in",13,DIM);
        gap(body);action(body,"＋  Add router profile",v->edit(-1));
        gap(body);selector=label(body,"",16,GOLD);tile(selector,PANEL);selector.setFocusable(true);selector.setOnClickListener(v->choose());
        search=field(body,"Search name, IP or assignment",state==null?"":state.getString("query",""));
        list=box(false);body.addView(list);
        search.addTextChangedListener(new TextWatcher(){
            public void onTextChanged(CharSequence s,int a,int b,int c){render();}
            public void beforeTextChanged(CharSequence s,int a,int b,int c){}
            public void afterTextChanged(Editable e){}
        });render();
    }
    protected void onSaveInstanceState(Bundle b){
        super.onSaveInstanceState(b);b.putString("project",project);if(search!=null)b.putString("query",search.getText().toString());
    }
    protected void onResume(){super.onResume();if(status!=null)refreshStatus();}
    void refreshStatus(){
        try{
            ConnectivityManager cm=getSystemService(ConnectivityManager.class);
            Network n=cm.getActiveNetwork();
            NetworkCapabilities c=cm.getNetworkCapabilities(n);
            LinkProperties p=cm.getLinkProperties(n);
            String message=c==null?"No active network":(c.hasTransport(NetworkCapabilities.TRANSPORT_VPN)?"VPN":c.hasTransport(NetworkCapabilities.TRANSPORT_WIFI)?"Wi-Fi":c.hasTransport(NetworkCapabilities.TRANSPORT_CELLULAR)?"Mobile":"Other network")
                +"   •   "+(c.hasCapability(NetworkCapabilities.NET_CAPABILITY_VALIDATED)?"Internet verified":"Internet unverified");
            status.setText("THIS PHONE    /    "+new java.text.SimpleDateFormat("HH:mm",Locale.getDefault()).format(new Date())+"\n"+message+"\n"+(p!=null && p.getHttpProxy()!=null?"HTTP proxy reported":"No HTTP proxy reported")+"   ·   Tap to refresh");
        }catch(RuntimeException e){status.setText("Network status unavailable  ·  Tap to retry");}
        status.setOnClickListener(v->refreshStatus());
    }
    Set<String> projects(){
        Set<String> values=new TreeSet<>();
        for(int i=0;i<entries.length();i++)values.add(entries.optJSONObject(i).optString("project"));
        return values;
    }
    void choose(){
        List<String> items=new ArrayList<>(projects());items.add(0,"All projects");
        new AlertDialog.Builder(this).setTitle("Filter by project").setItems(items.toArray(new String[0]),(d,i)->{
            project=i==0?null:items.get(i);render();
        }).show();
    }
    void render(){
        list.removeAllViews();Set<String> names=projects();
        if(project!=null&&!names.contains(project))project=null;
        selector.setText((project==null?"All projects ("+names.size()+")":project)+"    ▾");
        String q=search.getText().toString().trim().toLowerCase(Locale.ROOT);
        int count=0;
        for(int i=0;i<entries.length();i++){
            JSONObject r=entries.optJSONObject(i);String group=r.optString("project");
            if(project!=null&&!project.equals(group))continue;
            String ip=r.optString("address"),name=r.optString("name"),vpn=r.optString("vpn"),proxy=r.optString("proxy");
            if(!(group+" "+name+" "+ip+" "+vpn+" "+proxy).toLowerCase(Locale.ROOT).contains(q))continue;
            count++;final int index=i;gap(list);LinearLayout card=box(false);tile(card,PANEL);list.addView(card);
            label(card,group,13,GOLD);label(card,name,20,WHITE);label(card,ip,15,MINT).setTypeface(Typeface.MONOSPACE);
            label(card,"VPN    "+(vpn.isEmpty()?"Unassigned":vpn)+"\nProxy   "+(proxy.isEmpty()?"Unassigned":proxy),14,DIM);
            card.setFocusable(true);card.setOnClickListener(v->edit(index));
        }
        label(list,count==0?(entries.length()==0?"Add your first router to create a project.":"No profiles match."):(count+" shown    •    Tap a profile to edit"),14,DIM);
    }
    void edit(int index){
        JSONObject old=index<0?new JSONObject():entries.optJSONObject(index);
        ScrollView scroll=new ScrollView(this);LinearLayout form=box(false);scroll.addView(form);form.setPadding(dp(20),0,dp(20),0);
        String[] keys={"project","name","address","vpn","proxy"};
        String[] prompts={"Project","Router name or model","Router IP or hostname","VPN label (optional)","Proxy label (optional)"};
        EditText[] fields=new EditText[keys.length];
        label(form,"Labels only. Never enter passwords, keys or login URLs.",14,GOLD);
        for(int i=0;i<keys.length;i++){
            label(form,prompts[i],13,DIM);
            fields[i]=field(form,prompts[i],old.optString(keys[i],i==0 && project!=null?project:""));
        }
        AlertDialog.Builder builder=new AlertDialog.Builder(this).setTitle(index<0?"Add profile":"Edit profile").setView(scroll).setPositiveButton("Save",null).setNegativeButton("Cancel",null);
        if(index>=0)builder.setNeutralButton("Delete",null);
        AlertDialog d=builder.show();
        if(index>=0)d.getButton(-3).setOnClickListener(v->new AlertDialog.Builder(this).setMessage("Remove this profile from this phone?").setPositiveButton("Remove",(x,y)->{
            try{JSONArray next=new JSONArray(entries.toString());next.remove(index);save(next,d,project);}catch(JSONException e){fail();}
        }).setNegativeButton("Cancel",null).show());
        d.getButton(-1).setOnClickListener(v->{
            try{
                JSONObject r=new JSONObject();
                for(int i=0;i<keys.length;i++){
                    String value=fields[i].getText().toString().trim();
                    if(i<3&&value.isEmpty()){fields[i].setError("Required");return;}
                    if(value.contains("://")||value.contains("@")||(i==2&&!validAddress(value))){
                        fields[i].setError(i==2?"Enter an IPv4 address or hostname":"Use a label only");return;}
                    r.put(keys[i],value);
                }
                JSONArray next=new JSONArray(entries.toString());next.put(index<0?next.length():index,r);save(next,d,r.getString("project"));
            }catch(JSONException e){fail();}
        });
    }
    static boolean validAddress(String s){
        if(s.matches("[0-9.]+"))return android.util.Patterns.IP_ADDRESS.matcher(s).matches();
        return s.matches("(?i)[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?(?:[.][a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?)*");
    }
    void save(JSONArray next,AlertDialog d,String selected){
        if(!prefs.edit().putString("rows",next.toString()).commit()){fail();return;}
        entries=next;project=selected;search.setText("");render();d.dismiss();
    }
    void fail(){Toast.makeText(this,"Could not save changes",Toast.LENGTH_LONG).show();}
}
